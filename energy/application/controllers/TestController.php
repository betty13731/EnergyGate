<?php

class TestController extends TNA_Controller_Controller
{
    protected $_model_deps;
    public function cp1251_to_utf8_recursive($data)  
    {  
       if (is_array($data))  
       {  
           $d = array();  
           foreach ($data as $k => &$v)  
           {  
               $d[cp1251_to_utf8_recursive($k)] = cp1251_to_utf8_recursive($v);  
           }  
           return $d;  
       }  
       if (is_string($data)) return iconv('cp1251', 'utf-8//IGNORE//TRANSLIT', $data);  
       if (is_scalar($data) or is_null($data)) return $data;  
       #throw warning, if the $data is resource or object:  
       trigger_error('An array, scalar or null type expected, ' . gettype($data) . ' given!', E_USER_WARNING);  
       return $data;  
    } 
       public function utf8_to_cp1251_recursive($data)  
    {  
       if (is_array($data))  
       {  
           $d = array();  
           foreach ($data as $k => &$v)  
           {  
               $d[utf8_to_cp1251_recursive($k)] = utf8_to_cp1251_recursive($v);  
           }  
           return $d;  
       }  
       if (is_string($data)) return iconv('utf-8//IGNORE//TRANSLIT','cp1251', $data);  
       if (is_scalar($data) or is_null($data)) return $data;  
       #throw warning, if the $data is resource or object:  
       trigger_error('An array, scalar or null type expected, ' . gettype($data) . ' given!', E_USER_WARNING);  
       return $data;  
    } 
    public function listAction()
    {
        $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
    
        $this->view->page = isset($page) ? $page:1;
 	      if (!isset($dts)) {
	          $dts = date("Y-m-d"); 	
        }
        
        if ($dts >= date("Y-m-d"))
        {
           $dts = date("Y-m-d");
	         $dts = date("Y-m-d",strtotime("-1 days",strtotime($dts)));
        }
        $this->view->dts = $dts;
      
	      //$choice = '';
	      if (!isset($choice)) {
          $d = getdate();     
	        if ($d['mday'] < 11) {$choice = 'd1';}
	        if ($d['mday'] >= 11 and $d['mday'] < 21) {$choice = 'd2';}
	        if ($d['mday'] >= 21 and $d['mday'] <= 31) {$choice = 'm';}     
        }
        $source ='tree_schema';    
        $arch_date = '';   
        $model = $this->_getModelBlocktab();
        $archs = $model->getArchs($dts);
     
        foreach ($archs as $zap) {
            $choice = $zap['choice'];
            $source = 'arch_'.$source;    
            $arch_date = $zap['datetimestamp'];  
        }
                
        $data = $model->getTree($source,$choice, $arch_date,$dts); 
        $this->view->caption = 'СПП: Структура энергопотребления: '.($arch_date=='' ? 'Текущая' : 'Архивная: '.date('d-m-Y',strtotime($arch_date)));
        
        //$model_deps = $this->_getModelDeps();
      //  $source ='tree_schema';        
      //  $data = $model_deps->getTree();
           //sum power
        $type = 'power';       
     //   $point_data = $model_deps->getIndata($dts,$type);
       // $points = array();  
        $point_data = $model->getIndata($dts,$type,$source,$choice, $arch_date);   
        $items = array(); 
        foreach ($point_data as $point) {
                $items[$point['id']]['id']=$point['id'];
                $items[$point['id']]['addr']=$point['addr'];
                $items[$point['id']]['data']=$point['data'];
                $items[$point['id']]['auto']=$point['auto'];
                $items[$point['id']]['k']=$point['k'];
                $items[$point['id']]['parent']=0;
                $items[$point['id']]['doc_id']=100000;
                $items[$point['id']]['type']='point';
                $items[$point['id']]['klf']=$point['klf'];
                $items[$point['id']]['fl']= $point['k']==0 ? '':'c'; // koe const
                $items[$point['id']]['name']=$point['name'];
                $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
                $items[$point['id']]['ap'] = ($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'];
                $items[$point['id']]['cnst']=$point['cnst'];
                $items[$point['id']]['ap2'] = $point['ap2']!='' ? $point['ap2']:'-';
                $items[$point['id']]['ap3'] = $point['ap3']!='' ? $point['ap3']:'-';
                $items[$point['id']]['ap1'] = '-';
               // $items[$point['id']]['ap2'] = '-';
        }   
        //asort($items);
        //sum energy
        $type = 'energy';  
       // $point_data = $model_deps->getIndata($dts,$type);    
        $point_data = $model->getIndata($dts,$type,$source,$choice, $arch_date);     
         //   Zend_Debug::dump($data,'rrr');      
        foreach ($point_data as $point) {
                $items[$point['id']]['id']=$point['id'];
                $items[$point['id']]['addr']=$point['addr'];
                $items[$point['id']]['data']=$point['data'];
                $items[$point['id']]['auto']=$point['auto'];
                $items[$point['id']]['type']='point';
                $items[$point['id']]['doc_id']=100000;
                $items[$point['id']]['parent']=0;
                $items[$point['id']]['klf']=$point['klf'];
                $items[$point['id']]['k']=$point['k'];
                $items[$point['id']]['fl']= $point['k']==0 ? '':'c'; // koe const
                $items[$point['id']]['name']=$point['name'];
                $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
                $items[$point['id']]['ap'] = ($point['ap1']!='' and $point['ap2']!='' or $point['ap_c']!='') ? (($point['ap2']!='' ? $point['ap2']:0)-($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'])*$point['klf'] : 0;
                $items[$point['id']]['ap1'] = $point['ap1']!='' ? $point['ap1']:'-';
                $items[$point['id']]['ap2'] = $point['ap2']!='' ? $point['ap2']:'-';
                $items[$point['id']]['ap3'] = '-';
                $items[$point['id']]['cnst']=$point['cnst'];
        }  
     //   Zend_Debug::dump($items,'rrr');  
         //sum energy
       //  asort($items);
//         $type = 'energydata';  
//         $point_data = $model->getIndata($dts,$type,$source,$choice, $arch_date);   
//         //$point_data = $model_deps->getIndata($dts,$type);      
//         foreach ($point_data as $point) {
//                 $items[$point['id']]['id']=$point['id'];
//                 $items[$point['id']]['addr']=$point['addr'];
//                 $items[$point['id']]['data']=$point['data'];
//                 $items[$point['id']]['auto']=$point['auto'];
//                 $items[$point['id']]['type']='point';
//                 $items[$point['id']]['doc_id']=100000;
//                 $items[$point['id']]['k']=$point['k'];
//                 $items[$point['id']]['klf']=$point['klf'];
//                 $items[$point['id']]['parent']=0;
//                 $items[$point['id']]['fl']= $point['k']==0 ? '':'c'; // koe const
//                 $items[$point['id']]['name']=$point['name'];
//                 $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
//                 $items[$point['id']]['ap'] = ($point['ap1']!='' and $point['ap2']!='' or $point['ap_c']!='') ? (($point['ap2']!='' ? $point['ap2']:0)-($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'])*$point['klf'] : 0;
//                 $items[$point['id']]['ap1'] = $point['ap1']!=''?$point['ap1'] : '-';
//                 $items[$point['id']]['ap2'] = ($point['ap2']!='' ? $point['ap2']:'-');
//                 $items[$point['id']]['ap3'] = '-';
//                 $items[$point['id']]['cnst']=$point['cnst'];
//         }  
       // Zend_Debug::dump($points,'rrr');  
        asort($items);
      //расчет справки
        foreach ($data as $entry) {
                  if ($entry['doc_id'] != 300000) continue;   
                  if ($entry['type'] != 'point') {                             
                         $items[$entry['id']]['id']=$entry['id'];
                         $items[$entry['id']]['name']=$entry['name'] ;
                         $items[$entry['id']]['way']= '';
                         $items[$entry['id']]['type']=$entry['type'];
                         $items[$entry['id']]['doc_id']=$entry['doc_id'];
                         $items[$entry['id']]['type_id']=$entry['type_id'];
                         $items[$entry['id']]['parent']=$entry['parent']; 
                         $items[$entry['id']]['koe']=$entry['koe'];   
                         $items[$entry['id']]['addr']='';           
                       
                         $items[$entry['id']]['sign']=str_replace("in","+",$entry['sign']); 
                         $items[$entry['id']]['sign']=str_replace("out","-",$items[$entry['id']]['sign']);
                                        
                         $items[$entry['id']]['level']=$entry['level'];
                         $items[$entry['id']]['children']= array();
                       //  $items[$entry['id']]['refs']= array();
                         $items[$entry['id']]['ap_p'] = 0;
//                          if ($entry['parent']!= 0){
//                              $mm = $items[$entry['parent']]['children'];
//                              $mm[]=array('_reference'=> $entry['id']);
//                              $items[$entry['parent']]['children'] = $mm;
//                              $mm = $items[$entry['parent']]['refs'];
//                              $mm[]=array('_reference'=> $entry['id']);
//                              $items[$entry['parent']]['refs'] = $mm;
//                         }
                }
            }  
           
            foreach ($data as $entry) {
                  if ($entry['doc_id'] != 300000) continue;   
                  if ($entry['type'] == 'point') {                             
                          $items[$entry['id']]['id']=$entry['id'];
                          $items[$entry['id']]['name']=$entry['name'];
                          $items[$entry['id']]['way']= '';
                          $items[$entry['id']]['type']=$entry['type'];
                          $items[$entry['id']]['doc_id']=$entry['doc_id'];
                          $items[$entry['id']]['type_id']=$entry['type_id'];
                          $items[$entry['id']]['parent']=$entry['parent'];   
                          $items[$entry['id']]['sign']=str_replace("in","+",$entry['sign']); 
                          $items[$entry['id']]['sign']=str_replace("out","-",$items[$entry['id']]['sign']);                    
                          $items[$entry['id']]['level']=$entry['level']; 
                          $items[$entry['id']]['koe']=$entry['koe']; 
                          if ($items[$entry['id']]['sign']!='') {
                             $items[$entry['id']]['ap_p']= round($items[$entry['type_id']]['ap']*($items[$entry['type_id']]['k']==0 ?1: $items[$entry['type_id']]['k']),0);
                          //   $items[$entry['id']]['ap_p']= round($items[$entry['type_id']]['ap']*($items[$entry['type_id']]['k']==0 ?1: ($items[$entry['type_id']]['fl']=='p' ?1:$items[$entry['type_id']]['k'])),0);
                         //    $items[$entry['parent']]['ap_p'] =  $items[$entry['parent']]['ap_p']+$items[$entry['id']]['koe']*($items[$entry['id']]['sign']=='+' ? 1 :-1)*$items[$entry['id']]['ap_p'];
                          }  
//                           if ($entry['parent']!= 0) {
//                              $mm = $items[$entry['parent']]['children'];
//                              $mm[]=array('_reference'=> $entry['id']);
//                              sort($mm);
//                              $items[$entry['parent']]['children'] = $mm;                            
//                           }                           
              }
        }
            
      foreach ($items as $entry) {   
            if ($entry['doc_id'] == 100000) continue;   
            if ($entry['type']=='point') {
               $items[$entry['id']]['caption']=$items[$entry['type_id']]['name'];
               $items[$entry['id']]['addr']=$items[$entry['type_id']]['addr'];          
            }            
      }
      //  $ap_p = 1;
        foreach ($items as $entry) { 
           if ($entry['doc_id'] != 300000 ) continue;     
           if ($entry['type']=='point' and $entry['parent']!=0) {
               $parent = $entry['id'];
               $koe = $entry['koe']*($items[$entry['type_id']]['k']!=0?$items[$entry['type_id']]['k']:1);
        //       $k = $items[$entry['type_id']]['k'];
               $sign =$items[$entry['id']]['sign']=='+' ? 1 :-1;
          //     $ap_p = ($items[$entry['id']]['sign']=='+' ? 1 :-1);
               
               do {
                  $parent = $items[$parent]['parent'];
            //      $ap_p = round($koe*$ap_p,0);             
                //  $items[$parent]['ap_p'] =  $items[$parent]['ap_p']+$ap_p; 
                
                  $mm = $items[$parent]['children'];
                  $mm[]=array('_reference'=> $entry['type_id'],'sign'=> $sign > 0 ? '+' :'-','id'=>$entry['id'],'caption'=>$entry['caption'],'addr'=>$entry['addr'],'koe'=> $koe);
                  asort($mm);
                  $items[$parent]['children'] = $mm;
              //    $ap_p = ($items[$parent]['sign']=='-' ? -1 :1)*$ap_p;
                  $sign = ($items[$parent]['sign']=='-' ? -1 :1)*$sign;
                  $koe =$koe * ($items[$parent]['sign']!=''? $items[$parent]['koe'] :1);
                }  
                while ($items[$parent]['sign']!='');               
            }            
        }
        foreach ($items as $entry) { 
           if ($entry['doc_id'] != 300000 ) continue;     
           if ($entry['type']!='point' and $entry['parent']!=0) {
               $parent = $entry['id']; 
               $way = '';
               do {
                  $parent = $items[$parent]['parent'];
                 $way = $items[$parent]['name'].'&nbsp->'.$way;   
                 //$way = '&nbsp&nbsp&nbsp'.$way;   
                }  
                while ($items[$parent]['parent']!= 0);    
                $items[$entry['id']]['way'] =  $way;             
            }            
       }
    //    Zend_Debug::dump($items,'ddd');
//         $result = $model_deps->fetchEntries($dts);
         $group = 0;
         $grp = array();     
 
         foreach ($items as $entry){
// 	  
            if ($entry["type"] == 'group') {
           //  Zend_Debug::dump($entry,'ddd');
//              // Zend_Debug::dump( $grp[$group],'ddd');
// 
//               if ($group != 0) {        
//                 $grp[$group]["devices"] = $devices;
//               }
               $group = $entry["id"];
               $devices = array();
               $itog = 0;
               $device = 0;
               foreach ($entry["children"] as $child){
                    $device++;
                  
                    $devices[$device]["device"] = $child["_reference"];
                    $devices[$device]["sign"] = $child["sign"];
                    $devices[$device]["caption"] = $child["caption"];
                    $devices[$device]["addr"] = $child["addr"];
                    $devices[$device]['ap']= $items[$child["_reference"]]['ap']*$child['koe']*($child['sign']=='+' ?1 :-1) ;
                    $devices[$device]["k"] = round($child['koe'],2);//$items[$device]['k']==0 ?'1.00000': $items[$device]['k'];
                  //  $devices[$device]["sign"] =   $items[$child["_reference"]]["type_id"]; 
               
               // if ($entry["last_time"] != date('Y-m-d 00:00:00',strtotime($dts))) {
                 //  if ($entry["addr"] !=0)
                   //   $devices[$device]["error"] =  "Есть данные за ".$entry["last_time"];
                   //else
                     // $devices[$device]["error"] =  $entry["last_time"];
 
                //} 
                //else  $devices[$device]["error"] =  "Полный профиль";
                
                $itog += $devices[$device]['ap'];                    
              }  
             //   Zend_Debug::dump( $devices ,'ddd');
//            else   $grp[$group]["itog"] = "-"; 
           
         if (count($devices) != 0) {
               $grp[$group]["group_id"] = $group;     
               $grp[$group]["group_name"] =(count($devices)!=0 )?$entry["way"].'<strong>'.$entry["name"].'</strong>' : $entry["way"].$entry["name"];
               $grp[$group]["count"] = count($devices)!=0 ? '<strong>'.count($devices).'</strong>' : '';
               $grp[$group]["itog"] =  count($devices)!=0 ? '<strong>'.number_format($itog/1000,3).'</strong>': '';
               $grp[$group]["devices"] = $devices;             
         }
        }
        }
        //    Zend_Debug::dump($grp ,'ddd');
       	$paginator = Zend_Paginator::factory($grp);
       	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(3000);
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
    }

//     protected function _getModelDeps()
//     {
//         if (null === $this->_model_deps) {
//             require_once APPLICATION_PATH . '/models/Deps.php';
//             $this->_model_deps = new Model_Deps();
//         }
//         return $this->_model_deps;
//     }
     protected function _getModelBlocktab()
    {
        if (null === $this->_model_blocktab) {
            require_once APPLICATION_PATH . '/models/Blocktab.php';
            $this->_model_blocktab = new Model_Blocktab();
        }
        return $this->_model_blocktab;
    }
   }

