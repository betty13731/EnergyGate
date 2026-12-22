<?php

class LimitController extends TNA_Controller_Controller
{
    protected $_model_limit;
   
    //public function init()
    //{
        /* Initialize action controller here */
    //}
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
    public function getFormLimit($dts)
    {
        // здесь должен быть код для создания формы, приведенный выше
       // $this->view->headTitle('Зоны');
        $form = new Zend_Form();
        $form->setMethod('post');
    //  $form->setAttrib('accept-charset', 'utf-8');
                
    //    $id = $form->createElement('select', 'id');
        $model_limit = $this->_getModelLimit();
//        
//         $limit_id->setMultiOptions()
//                 ->setDecorators(     array(
//                                     'Label',
//                                     array(array('labelTd'=>'HtmlTag'),
//                                           array('tag'=>'td', 'class'=>'label_cell')),
//                                     array(array('elemTdOpen'=>'HtmlTag'),
//                                           array('tag'=>'td', 'openOnly'=>true,
//                                                 'class'=>'input_cell', 'placement'=>'append')),
//                                     'ViewHelper',
//                                     array('Errors', array('class' => 'wartosc','htmlElementStart'=>'fff'))  ,
//                                     'Description', 
//                                     array(array('elemTdClose'=>'HtmlTag'),
//                                           array('tag'=>'td', 'closeOnly'=>true, 'placement'=>'append')),
//                                     array(array('row' => 'HtmlTag'), array('tag' => 'tr'))))
//                 ->addValidator('int')
//                 ->addValidator('inArray', false, array(array_keys($zone_options)))
//                 ->setLabel('Лимит: ');       
       
        
        $time_options = array();
        $days_in_month = cal_days_in_month(CAL_GREGORIAN,date("m",strtotime($dts)),date("Y",strtotime($dts)));
       //    $days_in_month = cal_days_in_month(CAL_GREGORIAN,10,month(date("Y-m-d",strtotime(date("Y-m",strtotime($dts)).'-01 00:00:00'))),2020);
    
        for ($i=1;$i<=$days_in_month;$i++)
        { 
         // Zend_Debug::dump(date("Y-m",strtotime($dts)),'formData');
           $time_options[$i] = date("Y-m-d",strtotime(date("Y-m",strtotime($dts)).'-'.($i).' 00:00:00')); 
        }
        $datetimestamp = $form->createElement('select', 'datetimestamp');
        // $datetimestamp->setAttrib('accept-charset', 'utf-8');
        $ValidateInt = new Zend_Validate_Int();
        $ValidateInt->setLocale(new Zend_Locale('ru'));
        $datetimestamp->setLabel('Дата : ')
        ->setDecorators(     array('Label',
                                    array(array('labelTd'=>'HtmlTag'),
                                          array('tag'=>'td', 'class'=>'label_cell')),
                                    array(array('elemTdOpen'=>'HtmlTag'),
                                          array('tag'=>'td', 'openOnly'=>true,
                                                'class'=>'input_cell', 'placement'=>'append')),
                                    'ViewHelper',
                                    'Errors',
                                    'Description',
                                   // array(array('elemTdClose'=>'HtmlTag'),
                                     //     array('tag'=>'td','closeOnly'=>true, 'placement'=>'append')),                 
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr','openOnly'=>true,'placement'=>'prepend'))))
                 ->setMultiOptions($time_options)
           //     ->addValidator($ValidateInt)
                ->addValidator('inArray', false, array(array_keys($time_options))); 
                 $ValidateFloat = new Zend_Validate_Float();
          $ValidateFloat->setLocale(new Zend_Locale('auto'));
          $value = $form->createElement('text', 'value');
          $value->setLabel('Коэф-т : ')
                  ->setDecorators(     array('Label',
                                    array(array('labelTd'=>'HtmlTag'),
                                           array('tag'=>'td')),
                                     array(array('elemTdOpen'=>'HtmlTag'),
                                           array('tag'=>'td', 'openOnly'=>true,
                                                 'class'=>'input_cell', 'placement'=>'append')),
                                     'ViewHelper',
                                     'Errors',
                                     'Description',
                                     array(array('elemTdClose'=>'HtmlTag'),
                                           array('tag'=>'td','closeOnly'=>true, 'placement'=>'append')),                 
                                     array(array('row' => 'HtmlTag'), array('tag' => 'tr'))))
                 ->addFilters(array('StringTrim','StringToLower'))
                ->addValidator('StringLength',false,array(0, 10))
            //    ->addValidator($ValidateFloat)
                ;  
// Добавление элементов в форму:
      $form->addElement('hidden', 'id',array(
                'decorators'=>array('ViewHelper',
                                    array('HtmlTag',array('tag' => 'td')),
                                    //array('Label',array('tag' => 'td')), NO LABELS FOR BUTTONS
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr')))))
           ->addElement($datetimestamp)
           ->addElement($value)
       
             ->addElement('submit', 'Сохранить',array(
                'decorators'=>array('ViewHelper',
                                    array('HtmlTag',array('tag' => 'td')),
                                    //array('Label',array('tag' => 'td')), NO LABELS FOR BUTTONS
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr')))));
/*$form->setDecorators(array(
        'FormElements',
        array('HtmlTag', array('tag' => 'table')),
        'Form',
    ));*/
      
        return $form;
    }
  
    public function listAction()
    { 
        $this->getHelper('layout')->setLayout('PrintLayout');
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        
        $model_limit= $this->_getModelLimit();
        $days_in_month = cal_days_in_month(CAL_GREGORIAN,date("m",strtotime($dts)),date("Y",strtotime($dts)));
        
        $result = $model_limit->fetchEntries($dts);
        if (count($result, COUNT_RECURSIVE)==0)
        {              
                 for ($i=1;$i<=$days_in_month;$i++)
                 { 
                   $row = $model_limit->createRow();                
                   $row->datetimestamp = date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$i.' 00:00:00'));
                   $row->save();
                 }               
        }
        $result = $model_limit->fetchEntries($dts);
        $this->view->limit = $result;
      
        $items = array();
        $itogo =0;
        foreach ($result as $row) {
            $items[$row['datetimestamp']]['datetimestamp'] = date("Y-m-d",strtotime($row['datetimestamp']));
            $itogo =$itogo+$row['value'];
            $items[$row['datetimestamp']]['value'] = $row['value'];
            $items[$row['datetimestamp']]['value_avg'] = $row['value_avg'];
            $items[$row['datetimestamp']]['koe'] = $row['koe'];
            $items[$row['datetimestamp']]['itogo'] = $itogo;
        }
        $this->view->items =  $items; 
//         $result1 = $model_limit->getDispLaza($dts); 
//         $journal = array();
//         $current_day = (int)date('d',strtotime($dts));        
//         for ($i=1;$i<=$days_in_month;$i++)
//         {
//             $journal[$i]['id'] = $i;
//             $journal[$i]['ap1'] = 0;
//             $journal[$i]['ap2'] = 0;
//             $journal[$i]['ap3'] = 0;
//             $journal[$i]['sum1'] = ($i==1 or $i >=$current_day) ? 0 : $journal[$i-1]['sum1'];
//             $journal[$i]['sum2'] = ($i==1 or $i >=$current_day) ? 0 : $journal[$i-1]['sum2'];
//             $journal[$i]['sum3'] = ($i==1 or $i >=$current_day) ? 0 :  $journal[$i-1]['sum3'];
//             foreach ($result1 as $row) {
//                 if ($row['id']==$i)
//                 {
//                   $journal[$i]['ap1'] += $row['ap1'];
//                   $journal[$i]['ap2'] += $row['ap2'];
//                   $journal[$i]['ap3'] += $row['ap3'];
//                   $journal[$i]['sum1']+= $row['ap1'];
//                   $journal[$i]['sum2']+= $row['ap2'];
//                   $journal[$i]['sum3']+= $row['ap3'];
//                 }
//             }
//         }
//         $this->view->journal =  $journal; 
      //  Zend_Debug::dump($journal,'journal');
    }
    
    public function addLimitAction()   
    {   
        $dts = $this->_getParam('dts');
        $this->view->title = "Лимит на месяц";

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $model_limit = $this->_getModelLimit();
        $this->view->dts = $dts;
        $form = $this->getFormLimit($dts);
        $result = $model_limit->fetchEntries($dts);
        $itogo = 0;
     //   Zend_Debug::dump($result,'result');
        foreach ($result as $row) {
             $itogo = $itogo+$row['value_avg'];
        }
        
        $days_in_month = cal_days_in_month(CAL_GREGORIAN,date("m",strtotime($dts)),date("Y",strtotime($dts)));
        
        $form->value->setValue(number_format($itogo,2,'.', ''));
        $form->datetimestamp->setAttrib('hidden', true);
         $form->datetimestamp->setLabel('');
        $form->value->setLabel('Сумма : ');
        $this->view->form = $form;
        if ($this->_request->isPost()) {
            $formData = $this->_request->getPost();
            Zend_Debug::dump($formData,'formData');
            
            foreach($formData as $i =>$m) {       
            //  $formData[$i] = $this->utf8_to_cp1251_recursive($m);
                Zend_Debug::dump($formData[$i],'formData');
            }            
            if ($form->isValid($formData)) {
                
                $value_avg = $form->getValue('value')/$days_in_month;
             //   $model_limit = $this->_getModelLimit();
                      
                for ($i=1;$i<=$days_in_month;$i++)
                { 
                   $row = $model_limit->fetchRow(array('datetimestamp=?'=>date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$i.' 00:00:00')))); 
                   if (!$row)
                   {   
                      $row = $model_limit->createRow();
                      $row->datetimestamp = date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$i.' 00:00:00'));
                      $row->value = number_format(0,2);
                   }
                   $row->value_avg = $value_avg;
                   $row->value = $value_avg * $row->koe;
                   $row->save();
                }    
                $this->_redirect('/limit/list/dts/'.$dts);
            } else {
                $form->populate($formData);
            }
        }
    }
    public function editLimitAction()
    { 
        $dts = $this->_getParam('dts');
        $this->view->title = "Изменение лимита на электроэнергию ";

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;        
        $form = $this->getFormLimit($dts);
       //   Zend_Debug::dump($form,'form');
        $form->datetimestamp->setAttrib('disabled', true);
       
        $this->view->form = $form;
        $model_limit = $this->_getModelLimit();
        if ($this->_request->isPost()) {
            $formData = $this->_request->getPost();
                
            if ($form->isValid($formData)) {
                 
                //$model_limit = $this->_getModelLimit();
                $id = (int)$this->_request->getParam('id', 0);
                $datetimestamp = date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$id.' 00:00:00'));
      
                if (!$row = $model_limit->fetchRow(array('datetimestamp=?'=>$datetimestamp)))               
                {  
                   $row = $model_limit->createRow();
                }
               //   Zend_Debug::dump($row,'row');
                $row->koe = $form->getValue('value');
                $row->value = $row->value_avg * $row->koe;
                $row->save();
                $this->_redirect('/limit/list/dts/'.$dts);
            } else {
                $form->populate($formData);
            }
        }
        else {
           $id = (int)$this->_request->getParam('id', 0);
           $datetimestamp = date("Y-m-d 00:00:00",strtotime(date("Y-m",strtotime($dts)).'-'.$id.' 00:00:00'));
          
           if ($id > 0) {
             // Zend_Debug::dump($datetimestamp,'date');
             
              $limit_row = $model_limit->fetchRow(array('datetimestamp=?'=>$datetimestamp)); 
           //   Zend_Debug::dump($limit_row,'limit');
              if (!$limit_row)
              {   
                  $limit_row = $model_limit->createRow();
                  $limit_row->datetimestamp = $datetimestamp;
                  $limit_row->value = number_format(1,2,'.', '');
               }
               $form->populate(array('datetimestamp'=>($id),
                                     'id'=>$id,
                                     'value'=>$limit_row->koe));    
          }
       }
    }  
  
    protected function _getModelLimit()
    {
        if (null === $this->_model_limit) {
            require_once APPLICATION_PATH . '/models/Limit.php';
            $this->_model_limit = new Model_Limit();
        }
        return $this->_model_limit;
    }
}
