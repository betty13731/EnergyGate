<?php

class ZoneController extends TNA_Controller_Controller
{
    protected $_model_zone;
    protected $_model_tarif;

    //public function init()
    //{
        /* Initialize action controller here */
    //}
    public function getFormZone()
    {
        // здесь должен быть код для создания формы, приведенный выше
       // $this->view->headTitle('Зоны');
        $form = new Zend_Form();
        $form->setMethod('post');
        $form->setAttrib('accept-charset', 'utf-8');        
        $zone_id = $form->createElement('select', 'zone_id');
        $model_zone = $this->_getModelZone();
        $zone_options = $model_zone->fetchZones();
        $zone_id->setMultiOptions($zone_options)
                ->setDecorators(     array(
                                    'Label',
                                    array(array('labelTd'=>'HtmlTag'),
                                          array('tag'=>'td', 'class'=>'label_cell')),
                                    array(array('elemTdOpen'=>'HtmlTag'),
                                          array('tag'=>'td', 'openOnly'=>true,
                                                'class'=>'input_cell', 'placement'=>'append')),
                                    'ViewHelper',
                                    array('Errors', array('class' => 'wartosc','htmlElementStart'=>'fff'))  ,
                                    'Description', 
                                    array(array('elemTdClose'=>'HtmlTag'),
                                          array('tag'=>'td', 'closeOnly'=>true, 'placement'=>'append')),
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr'))))
                ->addValidator('int')
                ->addValidator('inArray', false, array(array_keys($zone_options)))
                ->setLabel('Зона: ');       
       
        
        $time_options = array();
        for ($i=0;$i<24;$i++)
        { 
           $time_options[$i] = date("H:i",strtotime(date("Y-m-d").$i.':00:00')); 
        }
        $time_beg = $form->createElement('select', 'time_beg');
        $time_beg->setLabel('Интервал : ')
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
               // ->addValidator('int')
                ->addValidator('inArray', false, array(array_keys($time_options))); 
        $time_end = $form->createElement('select', 'time_end');
        $time_end->setMultiOptions($time_options)
                     ->setDecorators( array(    
                                  //  array(array('elemTdOpen'=>'HtmlTag'),
                                    //      array('tag'=>'td', 'openOnly'=>true,
                                      //          'class'=>'input_cell', 'placement'=>'append')),
                                    'ViewHelper',
                                    'Errors',
                                    'Description',
                                    array(array('elemTdClose'=>'HtmlTag'),
                                          array('tag'=>'td', 'closeOnly'=>true,'placement'=>'append')),                 
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr','closeOnly'=>true,'placement'=>'append'))               
                                    ))
             //   ->addValidator('int')
                ->addValidator('inArray', false, array(array_keys($time_options)));     
// Добавление элементов в форму:
      $form->addElement('hidden', 'id',array(
                'decorators'=>array('ViewHelper',
                                    array('HtmlTag',array('tag' => 'td')),
                                    //array('Label',array('tag' => 'td')), NO LABELS FOR BUTTONS
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr')))))
           ->addElement($zone_id)
           ->addElement($time_beg)
           ->addElement($time_end)
             ->addElement('submit', 'submit',array(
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
    public function getFormTarif()
    {
        // здесь должен быть код для создания формы, приведенный выше
       // $this->view->headTitle('Зоны');
        $form = new Zend_Form();
        $form->setMethod('post');
      //  $form->setAttrib('accept-charset', 'utf-8');          
        $id = $form->createElement('select', 'id');
        $model_zone = $this->_getModelZone();
        $zone_options = $model_zone->fetchZones();
        $id->setMultiOptions($zone_options)
                ->setDecorators(     array(
                                    'Label',
                                    array(array('labelTd'=>'HtmlTag'),
                                          array('tag'=>'td', 'class'=>'label_cell')),
                                    array(array('elemTdOpen'=>'HtmlTag'),
                                          array('tag'=>'td', 'openOnly'=>true,
                                                'class'=>'input_cell', 'placement'=>'append')),
                                    'ViewHelper',
                                    array('Errors', array('class' => 'wartosc','htmlElementStart'=>'fff'))  ,
                                    'Description', 
                                    array(array('elemTdClose'=>'HtmlTag'),
                                          array('tag'=>'td', 'closeOnly'=>true, 'placement'=>'append')),
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr'))))
             //   ->addValidator('int')
                ->addValidator('inArray', false, array(array_keys($zone_options)))
                ->setLabel('Зона: ');    
       
        
        $ValidateFloat = new Zend_Validate_Float();
        $ValidateFloat->setLocale(new Zend_Locale('de_AT'));
        
        $rate_pl = $form->createElement('text', 'rate_pl');
        $rate_pl->setLabel('Тариф плановый : ')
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
               ->addValidator('StringLength',false,array(0, 6))
               ->addValidator($ValidateFloat)
               ; 
        $rate_fc = $form->createElement('text', 'rate_fc');
        $rate_fc->setLabel('Тариф фактический : ')
                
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
                                          array('tag'=>'td', 'closeOnly'=>true,'placement'=>'append')),                 
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr'))               
                                    ))
                 ->addFilters(array('StringTrim','StringToLower'))
                 ->addValidator('StringLength', false, array(0, 6))
                 ->addValidator($ValidateFloat)
               ;
// Добавление элементов в форму:
       $form->addElement($id)
            ->addElement($rate_pl)
            ->addElement($rate_fc)
            ->addElement('submit', 'submit',array(
                'decorators'=>array('ViewHelper',
                                    array('HtmlTag',array('tag' => 'td')),
                                    //array('Label',array('tag' => 'td')), NO LABELS FOR BUTTONS
                                    array(array('row' => 'HtmlTag'), array('tag' => 'tr')))));
    /*  $form->setDecorators(array(
        'FormElements',
        array('HtmlTag', array('tag' => 'table', 'class' => 'table-form')),
        'Form'
    ));*/
        return $form;
    }
    public function listAction()
    { 
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        $model_tarif = $this->_getModelTarif();
        $model_zone= $this->_getModelZone();
        
        $result = $model_zone->fetchEntries($dts);
        $this->view->zones = $result;
        $this->view->tarif = $model_tarif->fetchEntries($dts);
        $items = array();
        foreach ($result as $row) {
            $items[$row['zone_id']]['zone_id'] = $row['zone_id'];
            $items[$row['zone_id']]['caption'] = $row['caption'];
            $items[$row['zone_id']]['color'] = $row['color'];
            $items[$row['zone_id']]['count'] = (isset($items[$row['zone_id']]['count']) ? $items[$row['zone_id']]['count'] : 0) + 1;  
        }
        $this->view->items =  $items;  
    }
    
    public function addZoneAction()
    
    {   $dts = $this->_getParam('dts');
        $this->view->title = "Добавление интервала. Зоны электропотребления.";

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;
        $form = $this->getFormZone();
        $form->submit->setLabel('Insert');
 
        $this->view->form = $form;
 
        if ($this->_request->isPost()) {
            $formData = $this->_request->getPost();
           
            if ($form->isValid($formData)) {
                
                $model_zone = $this->_getModelZone();
               
                $row = $model_zone->createRow();
                $row->month_t = date('m',strtotime($dts));
                $row->year_t = date('Y',strtotime($dts));
                $row->zone_id = $form->getValue('zone_id');
                $row->time_beg = date("H:i:s",strtotime($dts.' '.$form->getValue('time_beg').':00:00'));
                $row->time_end = date("H:i:s",strtotime($dts.' '.$form->getValue('time_end').':00:00'));
                $row->save();
                $this->_redirect('/zone/list/dts/'.$dts);
            } else {
                $form->populate($formData);
            }
        }
    }
    public function editZoneAction()
    
    {   $this->view->title = "Изменение интервала. Зоны электропотребления.";
  
        $form = $this->getFormZone();
        $form->zone_id->setAttrib('disable','disable');

        $form->submit->setLabel('Изменить');
       
        $this->view->form = $form;
 
    if ($this->_request->isPost()) {
        $formData = $this->_request->getPost();
         Zend_Debug::dump($formData,'formData');
        if ($form->isValid($formData)) {
        
            $model_zone = $this->_getModelZone();
            $id = (int)$form->getValue('id');
            $row = $model_zone->fetchRow('timezone_id='.$id);
            $row->time_beg = date("H:i:s",strtotime($row->year_t.'-'.$row->month_t.'-01 '.$form->getValue('time_beg').':00:00'));
            $row->time_end = date("H:i:s",strtotime($row->year_t.'-'.$row->month_t.'-01 '.$form->getValue('time_end').':00:00'));
            $row->save();

         //   $this->_redirect('/zone/list/dts/'.date('Y-m-d',strtotime($row->year_t.'-'.$row->month_t.'-01 00:00:00')));
        } else {
            $form->populate($formData);
        }
    } else {

        $id = (int)$this->_request->getParam('id', 0);
        if ($id > 0) {
           $model_zone = $this->_getModelZone();
           $zone = $model_zone->fetchRow('timezone_id='.$id);
           $form->populate(array('id'=>$id, 
                                 'zone_id'=>$zone->zone_id,
                                 'time_beg'=>(int)$zone->time_beg,
                                 'time_end'=>(int)$zone->time_end));
           $this->view->dts = date('Y-m-d',strtotime($zone->year_t.'-'.$zone->month_t.'-01 00:00:00'));                      
        }
    }
    }
    
    public function deleteZoneAction()
    {
      	$this->_helper->layout()->disableLayout();
        $this->getHelper('ViewRenderer')->setNoRender();

        $request = $this->getRequest();
        $id = (int) $request->getParam('id');
        $model_zone = $this->_getModelZone();

        $row = $model_zone->fetchRow('timezone_id='.$id);
        $dts = date('Y-m-d',strtotime($row->year_t.'-'.$row->month_t.'-01 00:00:00')); 
        
        $model_zone->delete('timezone_id='.$id);

        $this->_redirect('/zone/list/dts/'.$dts);
    }

    public function addTarifAction()
    
    {   $dts = $this->_getParam('dts');
        $this->view->title = "Добавление тарифа на электроэнергию ";

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;
        $form = $this->getFormTarif();
        $form->submit->setLabel('Insert');
        $form->rate_pl->setValue(number_format(0,2));
        $form->rate_fc->setValue(number_format(0,2));
       
        $this->view->form = $form;
      //  Zend_Debug::dump($form,'form');
        if ($this->_request->isPost()) {
            $formData = $this->_request->getPost();
           // Zend_Debug::dump($formData,'formData');
            $t = $form->isValid($formData);
             
             Zend_Debug::dump($formData,'formData'); 
            if ($form->isValid($formData)) {
                $model_tarif = $this->_getModelTarif();
                
                $row = $model_tarif->createRow();
                $row->month_r = date('m',strtotime($dts));
                $row->year_r = date('Y',strtotime($dts));
                $row->zone_id = $form->getValue('id');
                $row->rate_pl = $form->getValue('rate_pl');
                $row->rate_fc = $form->getValue('rate_fc');
                $row->save();
                  Zend_Debug::dump($row,'ddd');
                $this->_redirect('/zone/list/dts/'.$dts);
            } else {
                $form->populate($formData);
            }
        }
        
    }
    public function editTarifAction()
    
    {   $dts = $this->_getParam('dts');
        $this->view->title = "Изменение тарифа на электроэнергию ";

 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;        
        $form = $this->getFormTarif();
        $form->id->setAttrib('disabled', true);
        $form->submit->setLabel('Изменить');
       
        $this->view->form = $form;
 
        if ($this->_request->isPost()) {
            $formData = $this->_request->getPost();
            
            if ($form->isValid($formData)) {
                 
                $model_tarif = $this->_getModelTarif();
                $id = (int)$this->_request->getParam('id', 0);
                
                if (!$row = $model_tarif->fetchRow(array('zone_id=?'=>$id,'year_r=?'=>date('Y',strtotime($dts)),'month_r=?'=>date('m',strtotime($dts)))))               
                {  
                   $row = $model_tarif->createRow();
                }
                
                $row->month_r = date('m',strtotime($dts));
                $row->year_r = date('Y',strtotime($dts));
                $row->zone_id = $id;
                $row->rate_pl = $form->getValue('rate_pl');
                $row->rate_fc = $form->getValue('rate_fc');
                $row->save();
                $this->_redirect('/zone/list/dts/'.$dts);
            } else {
                $form->populate($formData);
            }
        }
        else {

           $id = (int)$this->_request->getParam('id', 0);
           if ($id > 0) {
              $model_tarif = $this->_getModelTarif();
              $tarif_row = $model_tarif->fetchRow(array('zone_id=?'=>$id,'year_r=?'=>(int)date('Y',strtotime($dts)),'month_r=?'=>(int)date('m',strtotime($dts)))); 
              if (!$tarif_row)
              {   
                  $tarif_row = $model_tarif->createRow();
                  $tarif_row->year_r= date('Y',strtotime($dts));
                  $tarif_row->month_r = date('m',strtotime($dts));
                  $tarif_row->zone_id = $id;
                  $tarif_row->rate_pl = number_format(0,2);
                  $tarif_row->rate_fc = number_format(0,2);
              }
              $form->populate(array('id'=>$id,
                                 'rate_pl'=>$tarif_row->rate_pl,
                                 'rate_fc'=>$tarif_row->rate_fc));                      
           }
      }
    }
    
    public function deleteTarifAction()
    {
      	$this->_helper->layout()->disableLayout();
        $this->getHelper('ViewRenderer')->setNoRender();

        $request = $this->getRequest();
        $id = (int) $request->getParam('id');
        $dts = $request->getParam('dts');
        $model_tarif = $this->_getModelTarif();
        
        $model_tarif->delete(array('zone_id=?'=>$id,'year_r=?'=>(int)date('Y',strtotime($dts)),'month_r=?'=>(int)date('m',strtotime($dts))));

        $this->_redirect('/zone/list/dts/'.$dts);
    }
    protected function _getModelZone()
    {
        if (null === $this->_model_zone) {
            require_once APPLICATION_PATH . '/models/Zone.php';
            $this->_model_zone = new Model_Zone();
        }
        return $this->_model_zone;
    }
   

    protected function _getModelTarif()
    {
        if (null === $this->_model_tarif) {
            require_once APPLICATION_PATH . '/models/Tarif.php';
            $this->_model_tarif = new Model_Tarif();
        }
        return $this->_model_tarif;
    }
}
