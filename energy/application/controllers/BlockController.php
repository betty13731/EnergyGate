<?php

class BlockController extends TNA_Controller_Controller
{
    protected $_model_blocktab;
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
      //  $this->getHelper('layout')->setLayout('PrintLayout');
        $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
    
        $this->view->page = isset($page) ? $page:1;
 	      if (!isset($dts)) {
	          $dts = date("Y-m-d"); 	
        }
        
        if ($dts >= date("Y-m-d"))
        {
           $dts = date("Y-m-d",strtotime("-1 days",strtotime($dts)));$dts = date("Y-m-d");
	         $dts = date("Y-m-d",strtotime("-1 days",strtotime($dts)));
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
	      $this->view->headTitle('Баланс');
        $grp = array();

       	$paginator = Zend_Paginator::factory($grp);
       	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(3000);
        $this->view->paginator = $paginator;
	  }
	  public function getDataAction()   
    {   
        $date = $this->_getParam('date');
      	$this->_helper->layout()->disableLayout();      	
        $this->getHelper('ViewRenderer')->setNoRender();
        $model = $this->_getModelBlocktab();
       
        if (!isset($choice)) {
          $d = getdate();     
	        if ($d['mday'] < 11) {$choice = 'd1';}
	        if ($d['mday'] >= 11 and $d['mday'] < 21) {$choice = 'd2';}
	        if ($d['mday'] >= 21 and $d['mday'] <= 31) {$choice = 'm';}     
        }
        $source ='tree_schema';    
        $arch_date = '';   
  
        $archs = $model->getArchs($date);
     
        foreach ($archs as $zap) {
            $choice = $zap['choice'];
            $source = 'arch_'.$source;    
            $arch_date = $zap['datetimestamp'];  
        }
                
        $data = $model->getTree($source,$choice, $arch_date,$date);    
        $items = array(); 
           //sum power
        $type = 'power';       
        $point_data = $model->getIndata($date,$type,$source,$choice, $arch_date);
       // $points = array();     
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
                $items[$point['id']]['name']=$this->cp1251_to_utf8_recursive($point['name']);
                $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
                $items[$point['id']]['ap'] = ($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'];
                $items[$point['id']]['cnst']=$point['cnst'];
                $items[$point['id']]['ap2'] = $point['ap2']!='' ? $point['ap2']:'-';
                $items[$point['id']]['ap3'] = $point['ap3']!='' ? $point['ap3']:'-';
                $items[$point['id']]['ap1'] = '-';
                $items[$point['id']]['chart']='N'; 
               // $items[$point['id']]['ap2'] = '-';
        }   
        //asort($items);
        //sum energy
        $type = 'energy';  
        $point_data = $model->getIndata($date,$type,$source,$choice, $arch_date);      
        //    Zend_Debug::dump($point_data,'rrr');      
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
                $items[$point['id']]['name']=$this->cp1251_to_utf8_recursive($point['name']);
                $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
                $items[$point['id']]['ap'] = ($point['ap1']!='' and $point['ap2']!='' or $point['ap_c']!='') ? (($point['ap2']!='' ? $point['ap2']:0)-($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'])*$point['klf'] : 0;
                $items[$point['id']]['ap1'] = $point['ap1']!='' ? $point['ap1']:'-';
                $items[$point['id']]['ap2'] = $point['ap2']!='' ? $point['ap2']:'-';
                $items[$point['id']]['ap3'] = '-';
                $items[$point['id']]['cnst']=$point['cnst'];
                $items[$point['id']]['chart']='N'; 
        }  
     //   Zend_Debug::dump($items,'rrr');  
         //sum energy
       //  asort($items);
//         $type = 'energydata';  
//         $point_data = $model->getIndata($date,$type,$source,$choice, $arch_date);      
//        //    Zend_Debug::dump($point_data,'rrr');  
//         foreach ($point_data as $point) {
//                 $items[$point['id']]['id']=$point['id'];
//                 $items[$point['id']]['addr']=$point['addr'];
//                 $items[$point['id']]['data']=$point['data'];
//                 $items[$point['id']]['auto']=$point['auto'];
//                 $items[$point['id']]['type']='point';
//                 $items[$point['id']]['doc_id']=100000;
//                 $items[$point['id']]['parent']=0;
//                 $items[$point['id']]['k']=$point['k'];
//                 $items[$point['id']]['klf']=$point['klf'];
//                 $items[$point['id']]['parent']=0;
//                 $items[$point['id']]['fl']= $point['k']==0 ? '':'c'; // koe const
//                 $items[$point['id']]['name']=$this->cp1251_to_utf8_recursive($point['name']);
//                 $items[$point['id']]['ap_c']=$point['ap_c']!=''? $point['ap_c'] :0 ;
//                 $items[$point['id']]['ap'] = ($point['ap1']!='' and $point['ap2']!='' or $point['ap_c']!='') ? (($point['ap2']!='' ? $point['ap2']:0)-($point['ap1']!=''?$point['ap1'] :0)+ $items[$point['id']]['ap_c'])*$point['klf'] : 0;
//                 $items[$point['id']]['ap1'] = $point['ap1']!=''?$point['ap1'] : '-';
//                 $items[$point['id']]['ap2'] = ($point['ap2']!='' ? $point['ap2']:'-');
//                 $items[$point['id']]['ap3'] = '-';
//                 $items[$point['id']]['cnst']=$point['cnst'];
//                 $items[$point['id']]['chart']='N';   
//         }  
       // Zend_Debug::dump($points,'rrr');  
        asort($items);
         //расчет справки
        foreach ($data as $entry) {
                  if ($entry['doc_id'] != 200000) continue;   
                  if ($entry['type'] != 'point') {                             
                         $items[$entry['id']]['id']=$entry['id'];
                         $items[$entry['id']]['name']=$this->cp1251_to_utf8_recursive($entry['name']) ;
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
                         $items[$entry['id']]['ap_p'] = 0;
                         $items[$entry['id']]['chart']=$entry['chart'];   
                }
            }  
           
            foreach ($data as $entry) {
                  if ($entry['doc_id'] != 200000) continue;   
                  if ($entry['type'] == 'point' and $entry['sign']=='in') { 
                          // echo   $entry['type'].'-'. $entry['type']                          
                          $items[$entry['id']]['id']=$entry['id'];
                          $items[$entry['id']]['name']=$this->cp1251_to_utf8_recursive($entry['name']);
                          $items[$entry['id']]['way']= '';
                          $items[$entry['id']]['type']=$entry['type'];
                          $items[$entry['id']]['doc_id']=$entry['doc_id'];
                          $items[$entry['id']]['type_id']=$entry['type_id'];
                          $items[$entry['id']]['parent']=$entry['parent'];   
                          $items[$entry['id']]['sign']=str_replace("in","+",$entry['sign']); 
                          $items[$entry['id']]['sign']=str_replace("out","-",$items[$entry['id']]['sign']);                    
                          $items[$entry['id']]['level']=$entry['level']; 
                          $items[$entry['id']]['koe']=$entry['koe'];                         
                          $items[$entry['id']]['ap_p']= round($items[$entry['type_id']]['ap']*($items[$entry['type_id']]['k']==0 ?1: $items[$entry['type_id']]['k']),0);
                          $items[$entry['id']]['chart']=$entry['chart'];   
               }
        }
      //расчет справки
        foreach ($data as $entry) {
                  if ($entry['doc_id'] != 300000) continue;   
                  if ($entry['type'] != 'point') {                             
                         $items[$entry['id']]['id']=$entry['id'];
                         $items[$entry['id']]['name']=$this->cp1251_to_utf8_recursive($entry['name']) ;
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
                         $items[$entry['id']]['ap_p'] = 0;
                         $items[$entry['id']]['chart']=$entry['chart'];   
                }
            }  
           
            foreach ($data as $entry) {
                  if ($entry['doc_id'] != 300000) continue;   
                  if ($entry['type'] == 'point') {                             
                          $items[$entry['id']]['id']=$entry['id'];
                          $items[$entry['id']]['name']=$this->cp1251_to_utf8_recursive($entry['name']);
                          $items[$entry['id']]['way']= '';
                          $items[$entry['id']]['type']=$entry['type'];
                          $items[$entry['id']]['doc_id']=$entry['doc_id'];
                          $items[$entry['id']]['type_id']=$entry['type_id'];
                          $items[$entry['id']]['parent']=$entry['parent'];   
                          $items[$entry['id']]['sign']=str_replace("in","+",$entry['sign']); 
                          $items[$entry['id']]['sign']=str_replace("out","-",$items[$entry['id']]['sign']);                    
                          $items[$entry['id']]['level']=$entry['level']; 
                          $items[$entry['id']]['koe']=$entry['koe']; 
                          $items[$entry['id']]['chart']=$entry['chart'];   
                          $items[$entry['id']]['ap_p']= round($items[$entry['type_id']]['ap']*($items[$entry['type_id']]['k']==0 ?1: $items[$entry['type_id']]['k']),0);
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
               $sign =$items[$entry['id']]['sign']=='+' ? 1 :-1;
               do {
                  $parent = $items[$parent]['parent'];
                  $mm = $items[$parent]['children'];
                  $mm[]=array('_reference'=> $entry['type_id'],'sign'=> $sign > 0 ? '+' :'-','id'=>$entry['id'],'caption'=>$entry['caption'],'addr'=>$entry['addr'],'koe'=> $koe);
                  sort($mm);
                  $items[$parent]['children'] = $mm;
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
                }  
                while ($items[$parent]['parent']!= 0);    
                $items[$entry['id']]['way'] =  $way;             
            }            
         }
         foreach ($items as $entry) { 
           if ($entry['doc_id'] != 200000 ) continue;     
           if ($entry['type']=='point' and $entry['parent']!=0) {
               $parent = $entry['id'];
               $koe = $entry['koe']*($items[$entry['type_id']]['k']!=0?$items[$entry['type_id']]['k']:1);
               $sign =$items[$entry['id']]['sign']=='+' ? 1 :-1;
               do {
                  $parent = $items[$parent]['parent'];
                  $mm = $items[$parent]['children'];
                  $mm[]=array('_reference'=> $entry['type_id'],'sign'=> $sign > 0 ? '+' :'-','id'=>$entry['id'],'caption'=>$entry['caption'],'addr'=>$entry['addr'],'koe'=> $koe);
                  sort($mm);
                  $items[$parent]['children'] = $mm;
                  $sign = ($items[$parent]['sign']=='-' ? -1 :1)*$sign;
                  $koe =$koe * ($items[$parent]['sign']!=''? $items[$parent]['koe'] :1);
                }  
                while ($items[$parent]['sign']!='');               
            }            
        }
        foreach ($items as $entry) { 
           if ($entry['doc_id'] != 200000 ) continue;     
           if ($entry['type']!='point' and $entry['parent']!=0) {
               $parent = $entry['id']; 
               $way = '';
               do {
                  $parent = $items[$parent]['parent'];
                 $way = $items[$parent]['name'].'&nbsp->'.$way;   
                }  
                while ($items[$parent]['parent']!= 0);    
                $items[$entry['id']]['way'] =  $way;             
            }            
        }
        //расчет итогов
        foreach ($data as $entry) {
                  if ($entry['doc_id'] != 400000) continue;   
                  if ($entry['type'] != 'point') {                             
                         $items[$entry['id']]['id']=$entry['id'];
                         $items[$entry['id']]['name']=$this->cp1251_to_utf8_recursive($entry['name']);
                         $items[$entry['id']]['type']=$entry['type'];
                         $items[$entry['id']]['doc_id']=$entry['doc_id'];
                         $items[$entry['id']]['type_id']=$entry['type_id'];
                         $items[$entry['id']]['parent']=$entry['parent']; 
                         $items[$entry['id']]['koe']=$entry['koe'];   
                         $items[$entry['id']]['addr']='';           
                         $items[$entry['id']]['tag']=$entry['tag']; 
                         $items[$entry['id']]['sign']=str_replace("in","+",$entry['sign']); 
                         $items[$entry['id']]['sign']=str_replace("out","-",$items[$entry['id']]['sign']);
                                        
                         $items[$entry['id']]['level']=$entry['level'];
                         $items[$entry['id']]['ap_p']= 0;
                         $items[$entry['id']]['children']= array();
                         $items[$entry['id']]['chart']=$entry['chart'];      
                         if ($entry['parent']!= 0 and $items[$entry['id']]['type_id'] != 200939){
                             $mm = $items[$entry['parent']]['children'];
                             $mm[]=array('_reference'=> $entry['id']);
                             $items[$entry['parent']]['children'] = $mm;
                           
                        }
                         if (isset($items[$entry['id']]['type_id'])) 
                         {
                                if ($items[$entry['id']]['type_id'] == 200939)
                                {
                                   foreach ($items as $group2){ 	  
                                        if ($group2['type'] == 'group' and $group2['parent'] ==0 and $group2["doc_id"] ==300000 and count($group2['children'])!=0) 
                                        {
                                           $mm = $items[$entry['parent']]['children'];
                                           $mm[]=array('_reference'=> $group2['id']);
                                           $items[$entry['parent']]['children'] = $mm;
                                           $items[$group2['id']]["parent"] =  $items[$entry['id']]['parent']; 
                                           $items[$group2['id']]["doc_id"] =  $items[$entry['id']]['doc_id']; 
                                           $items[$group2['id']]['level'] =  $items[$entry['id']]['level']+1;      
                                           $items[$group2['id']]['sign'] =  $items[$entry['id']]['sign'];   
                                           $items[$group2['id']]['koe'] =  $items[$entry['id']]['koe'];   
                                           $items[$group2['id']]['chart'] =  $items[$entry['id']]['chart'];                                         
                                        }
                                   }
                                   $items[$entry['id']]['chart'] = 'N'; 
                                //   Zend_Debug::dump($items[$entry['id']],'ddd');
                                }
                                else {
                                   $items[$entry['id']]['children'] = $items[$entry['type_id']]['children'];
                                  // Zend_Debug::dump($items[$entry['id']],'ddd');  
                                }
                         }                        
                }
           }  
           $i = 0;	  
           foreach ($items as $group2){ 
            
              if ($group2["doc_id"]==400000 and count($group2['children'])!=0 and $group2["type"]=='group')
              { 
                  
                    $reset = false;
                    $devices = array();
                    sort($items[$group2['id']]['children']);
                    foreach($group2['children'] as $reference)
                    {               
                        if ($items[$reference['_reference']]['doc_id']==100000)
                        {
                           $i++;
                           $device = $i+4000000;
                           $mm = $devices;
                           $mm[]=array('_reference'=>  $device);
                           $devices = $mm;
                           $items[$device]['id'] =$device;
                           $items[$device]['name']=$items[$reference['_reference']]['name'];
                           $items[$device]['type']=$items[$reference['_reference']]['type'];
                           $items[$device]['doc_id']=$group2['doc_id'];
                           $items[$device]['type_id']=$reference['_reference'];
                           $items[$device]['parent']=$group2['id']; 
                           $items[$device]['koe']=round($reference['koe'],2);   
                           $items[$device]['addr']=$reference['addr'];           
                           $items[$device]['tag']=''; 
                           $items[$device]['sign']= $reference['sign']; 
                           $items[$device]['ap_p']=  $items[ $reference["_reference"]]['ap']* $reference['koe']*( $reference['sign']=='+' ?1 :-1);                 
                           $items[$device]['level']=5;
                          // $items[$device]['children']= array();
                           $reset = true;
                        }
                    }
                    if ($reset) $items[$group2['id']]['children']= $devices;
                     //  Zend_Debug::dump($items[$group2['id']] ,'ddd');  
              }                 
           }
          
           foreach ($items as $entry) { 
           if ($entry['doc_id'] != 400000 ) continue;     
           if ($entry['type']=='point' and $entry['parent']!=0 ) {      
             //      Zend_Debug::dump($entry ,'ddd');          
               $parent = $entry['id'];
               $koe = 1;
               $sign =$items[$parent]['sign']=='+' ? 1 :-1;
               $ap_p =$items[$parent]['ap_p'];
            //      echo $ap_p.'-'.$koe.'<br/>';     
               do {
                  $parent = $items[$parent]['parent'];  
                  $ap_p = $koe*$ap_p;                       
                  $items[$parent]['ap_p'] =  $items[$parent]['ap_p']+$ap_p; 
                  $sign =$items[$parent]['sign']=='+' ? 1 :-1;
                  $ap_p = $sign*$ap_p;
                  $koe =$koe * ($items[$parent]['sign']!=''? $items[$parent]['koe'] :1);
                }  
                while ($items[$parent]['sign']!= '');
            }            
         }
         
          foreach ($items as $entry) { 
             if ($entry['doc_id'] != 400000 or $entry['type']!='group') continue;     
             $items[$entry['id']]['ap_p']=round($items[$entry['id']]['ap_p'],0);
             if ( $items[$entry['id']]['chart']=='Y'){
                $items[$entry['id']]['chartlabel']= $entry['name'].', '.number_format($items[$entry['id']]['ap_p'],0,'.',' ').' кВт, ';
                $items[$entry['id']]['chartlabel1']= $entry['name'].', '.round($items[$entry['id']]['ap_p']*100/$items[300003]['ap_p'],2).'%';
                $items[$entry['id']]['proc']= round($items[$entry['id']]['ap_p']*100/$items[300003]['ap_p'],2);
             }  
             if ($entry['id'] == 300001)  {  $items[$entry['id']]['charttitle']= 'Структура энергопотребления: '.($arch_date=='' ? 'Текущая' : 'Архивная: '.date('d-m-Y',strtotime($arch_date)));  }
          } 
     
           $dojoData= new Zend_Dojo_Data('id',$items,'name');
           echo $dojoData;
    }

    protected function _getModelBlocktab()
    {
        if (null === $this->_model_blocktab) {
            require_once APPLICATION_PATH . '/models/Blocktab.php';
            $this->_model_blocktab = new Model_Blocktab();
        }
        return $this->_model_blocktab;
    }
}
